document.addEventListener('DOMContentLoaded', () => {
    if (window.lucide) lucide.createIcons();

    const sidebar = document.getElementById('appSidebar');
    const backdrop = document.querySelector('.mobile-backdrop');
    const sidebarToggles = document.querySelectorAll('[data-sidebar-toggle]');
    const setToggleExpanded = () => {
        const expanded = window.innerWidth <= 991
            ? sidebar?.classList.contains('open') === true
            : !document.body.classList.contains('sidebar-hidden');
        sidebarToggles.forEach(toggle => toggle.setAttribute('aria-expanded', expanded.toString()));
    };

    if (window.innerWidth > 991 && localStorage.getItem('resqnet-sidebar-hidden') === 'true') {
        document.body.classList.add('sidebar-hidden');
    }
    setToggleExpanded();

    sidebarToggles.forEach(button => {
        button.addEventListener('click', () => {
            if (window.innerWidth <= 991) {
                sidebar?.classList.toggle('open');
                backdrop?.classList.toggle('open');
            } else {
                document.body.classList.toggle('sidebar-hidden');
                localStorage.setItem('resqnet-sidebar-hidden', document.body.classList.contains('sidebar-hidden').toString());
            }
            setToggleExpanded();
        });
    });

    window.addEventListener('resize', () => {
        if (window.innerWidth > 991) {
            sidebar?.classList.remove('open');
            backdrop?.classList.remove('open');
        }
        setToggleExpanded();
    });

    document.querySelectorAll('[data-table-filter]').forEach(input => {
        input.addEventListener('input', () => {
            const table = document.getElementById(input.dataset.tableFilter);
            table?.querySelectorAll('tbody tr').forEach(row => row.hidden = !row.textContent.toLowerCase().includes(input.value.toLowerCase()));
        });
    });

    document.querySelectorAll('.side-nav a').forEach(link => link.addEventListener('click', () => {
        sidebar?.classList.remove('open');
        backdrop?.classList.remove('open');
    }));

    const search = document.getElementById('globalSearch');
    search?.addEventListener('keydown', event => {
        if (search.dataset.dashboardAgencySearch === 'true') return;
        if (event.key === 'Enter' && search.value.trim()) {
            const query = encodeURIComponent(search.value.trim());
            window.location.href = `/Agency/Index?search=${query}`;
        }
    });

    document.querySelectorAll('[data-clock]').forEach(clock => {
        const update = () => clock.textContent = new Date().toLocaleString([], { hour: '2-digit', minute: '2-digit', hour12: false }) + ' IST';
        update();
        setInterval(update, 30000);
    });
});
